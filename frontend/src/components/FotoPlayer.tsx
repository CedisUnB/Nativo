import React, { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  DimensionValue,
  Image,
  StyleSheet,
  Text,
  TouchableOpacity,
  View,
} from 'react-native';

interface FotoPlayerProps {
  uri: string;
  width?: DimensionValue;
  height?: number;
  onExcluir?: () => void;
}

export const FotoPlayer = ({ uri, width = '100%', height = 200, onExcluir }: FotoPlayerProps) => {
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState(false);

  useEffect(() => {
    setCarregando(true);
    setErro(false);
  }, [uri]);

  return (
    <View
      style={{
        width,
        height,
        marginBottom: 6,
        marginTop: 20,
        position: 'relative',
        borderRadius: 8,
        overflow: 'hidden',
        backgroundColor: '#eee',
      }}
    >
      <Image
        source={{ uri }}
        style={{ width: '100%', height: '100%' }}
        resizeMode="cover"
        onLoadStart={() => {
          setCarregando(true);
          setErro(false);
        }}
        onLoad={() => setCarregando(false)}
        onLoadEnd={() => setCarregando(false)}
        onError={() => {
          setCarregando(false);
          setErro(true);
        }}
      />

      {carregando && (
        <View style={styles.overlay}>
          <ActivityIndicator size="large" color="#043222" />
        </View>
      )}

      {erro && !carregando && (
        <View style={styles.overlay}>
          <Text style={styles.erroText}>Não foi possível carregar a imagem</Text>
        </View>
      )}

      {onExcluir && (
        <TouchableOpacity
          onPress={onExcluir}
          style={{
            position: 'absolute',
            top: 8,
            right: 8,
            backgroundColor: 'rgba(0,0,0,0.6)',
            width: 30,
            height: 30,
            borderRadius: 15,
            justifyContent: 'center',
            alignItems: 'center',
            zIndex: 10,
          }}
        >
          <Text style={{ color: '#fff', fontWeight: 'bold' }}>X</Text>
        </TouchableOpacity>
      )}
    </View>
  );
};

const styles = StyleSheet.create({
  overlay: {
    ...StyleSheet.absoluteFillObject,
    justifyContent: 'center',
    alignItems: 'center',
    backgroundColor: 'rgba(238, 238, 238, 0.75)',
  },
  erroText: {
    color: '#666',
    fontSize: 13,
  },
});